import java.util.Scanner;

public class Main {
    public static void main(String[] args) {
        Scanner sc = new Scanner(System.in);
        int n = sc.nextInt();
        int[] nums = new int[n];
        for (int i = 0; i < n; i++) nums[i] = sc.nextInt();

        int largest = {{blank:1}};
        for ({{blank:2}}) {
            if (nums[i] > largest) {
                {{blank:3}}
            }
        }
        System.out.println(largest);
    }
}
